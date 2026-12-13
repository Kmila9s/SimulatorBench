-- Ejerce: decodificador de instrucciones de una CPU didactica: opcode de 4 bits a senales de control con case y when others.
library ieee;
use ieee.std_logic_1164.all;

entity dc_opcode_ctrl is
  port (
    opcode   : in  std_logic_vector(3 downto 0);
    alu_op   : out std_logic_vector(2 downto 0);
    reg_we   : out std_logic;
    mem_rd   : out std_logic;
    mem_wr   : out std_logic;
    branch   : out std_logic;
    imm_sel  : out std_logic;
    illegal  : out std_logic
  );
end entity dc_opcode_ctrl;

architecture rtl of dc_opcode_ctrl is
begin
  process (all)
  begin
    alu_op  <= "000";
    reg_we  <= '0';
    mem_rd  <= '0';
    mem_wr  <= '0';
    branch  <= '0';
    imm_sel <= '0';
    illegal <= '0';
    case opcode is
      when "0000" => null;                                       -- NOP
      when "0001" => alu_op <= "000"; reg_we <= '1';             -- ADD
      when "0010" => alu_op <= "001"; reg_we <= '1';             -- SUB
      when "0011" => alu_op <= "010"; reg_we <= '1';             -- AND
      when "0100" => alu_op <= "011"; reg_we <= '1';             -- OR
      when "0101" => alu_op <= "100"; reg_we <= '1';             -- XOR
      when "0110" => alu_op <= "000"; reg_we <= '1'; imm_sel <= '1';  -- ADDI
      when "0111" => alu_op <= "000"; reg_we <= '1'; mem_rd <= '1'; imm_sel <= '1';  -- LOAD
      when "1000" => alu_op <= "000"; mem_wr <= '1'; imm_sel <= '1';  -- STORE
      when "1001" => alu_op <= "001"; branch <= '1';             -- BEQ
      when "1010" => alu_op <= "101"; reg_we <= '1';             -- SHL
      when "1011" => alu_op <= "110"; reg_we <= '1';             -- SHR
      when others => illegal <= '1';
    end case;
  end process;
end architecture rtl;
